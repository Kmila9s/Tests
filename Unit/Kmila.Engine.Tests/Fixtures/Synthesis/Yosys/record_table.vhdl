library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity record_table is
  port (clk : in std_logic;
        we  : in std_logic;
        wa, ra : in std_logic_vector(3 downto 0);
        wd  : in std_logic_vector(15 downto 0);
        hit : out std_logic;
        q   : out std_logic_vector(15 downto 0));
end entity;

architecture rtl of record_table is
  type entry is record
    valid  : std_logic;
    target : std_logic_vector(15 downto 0);
  end record;
  type table is array (0 to 15) of entry;
  signal t : table;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        t(to_integer(unsigned(wa))).valid <= '1';
        t(to_integer(unsigned(wa))).target <= wd;
      end if;
    end if;
  end process;
  hit <= t(to_integer(unsigned(ra))).valid;
  q   <= t(to_integer(unsigned(ra))).target;
end architecture;
