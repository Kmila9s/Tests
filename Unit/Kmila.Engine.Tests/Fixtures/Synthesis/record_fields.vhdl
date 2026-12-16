library ieee;
use ieee.std_logic_1164.all;

entity record_fields is
  port (clk : in std_logic;
        we  : in std_logic;
        wd  : in std_logic_vector(15 downto 0);
        hit : out std_logic;
        q   : out std_logic_vector(15 downto 0));
end entity;

architecture rtl of record_fields is
  type entry is record
    valid  : std_logic;
    target : std_logic_vector(15 downto 0);
  end record;
  signal r : entry;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        r.valid <= '1';
        r.target <= wd;
      end if;
    end if;
  end process;
  hit <= r.valid;
  q   <= r.target;
end architecture;
