library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

-- One word of a table read by a combinational and a clocked process at the same index: one multiplexer.
entity shared_read is
  port (clk  : in std_logic;
        we   : in std_logic;
        wa   : in std_logic_vector(3 downto 0);
        wd   : in std_logic_vector(7 downto 0);
        ra   : in std_logic_vector(3 downto 0);
        now  : out std_logic_vector(7 downto 0);
        last : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of shared_read is
  type table is array (0 to 15) of std_logic_vector(7 downto 0);
  signal t : table;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        t(to_integer(unsigned(wa))) <= wd;
      end if;
      last <= t(to_integer(unsigned(ra)));
    end if;
  end process;
  process (t, ra)
  begin
    now <= t(to_integer(unsigned(ra)));
  end process;
end architecture;
