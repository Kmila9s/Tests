-- v3.2.7 L6 (own design, MIT): a register file of 2 banks x 4 words x 8 bits (an array of arrays), cleared by a reset
-- loop (fixed indexes: registers, as ghdl synth keeps them) and written at a bank and address read while running; one
-- read port. yosys gives each word a clock enable from its decoder and maps the read as a multiplexer of the words.
library ieee; use ieee.std_logic_1164.all; use ieee.numeric_std.all;
entity regfile2d is
  port (clk, rst, we : in std_logic;
        bank, rbank : in std_logic;
        addr, raddr : in std_logic_vector(1 downto 0);
        d : in std_logic_vector(7 downto 0);
        q : out std_logic_vector(7 downto 0));
end;
architecture rtl of regfile2d is
  type words_t is array (0 to 3) of std_logic_vector(7 downto 0);
  type banks_t is array (0 to 1) of words_t;
  signal banks : banks_t;
begin
  process (clk, rst) begin
    if rst = '1' then
      for b in 0 to 1 loop
        for w in 0 to 3 loop
          banks(b)(w) <= (others => '0');
        end loop;
      end loop;
    elsif rising_edge(clk) then
      if we = '1' then
        if bank = '1' then
          banks(1)(to_integer(unsigned(addr))) <= d;
        else
          banks(0)(to_integer(unsigned(addr))) <= d;
        end if;
      end if;
    end if;
  end process;
  q <= banks(1)(to_integer(unsigned(raddr))) when rbank = '1' else banks(0)(to_integer(unsigned(raddr)));
end;
